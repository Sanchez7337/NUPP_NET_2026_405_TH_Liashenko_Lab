using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Library.Infrastructure;
using Library.Infrastructure.Models;

namespace Library.MVC.Controllers
{
    public class MagazinesController : Controller
    {
        private readonly LibraryContext _context;

        public MagazinesController(LibraryContext context)
        {
            _context = context;
        }

        // GET: Magazines
        public async Task<IActionResult> Index()
        {
            return View(await _context.Magazines.OrderBy(item => item.Id).ToListAsync());
        }

        // GET: Magazines/Details/5
        public async Task<IActionResult> Details(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var magazineModel = await _context.Magazines
                .FirstOrDefaultAsync(m => m.Id == id);
            if (magazineModel == null)
            {
                return NotFound();
            }

            return View(magazineModel);
        }

        // GET: Magazines/Create
        public IActionResult Create()
        {
            return View();
        }

        // POST: Magazines/Create
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create([Bind("IssueNumber,Title,PublicationYear,IsAvailable")] MagazineModel magazineModel)
        {
            if (ModelState.IsValid)
            {
                try
                {
                    _context.Add(magazineModel);
                    await _context.SaveChangesAsync();
                    return RedirectToAction(nameof(Index));
                }
                catch (DbUpdateException exception)
                {
                    ModelState.AddModelError(string.Empty,
                        "База відхилила запис: " + (exception.InnerException?.Message ?? exception.Message));
                }
            }
            return View(magazineModel);
        }

        // GET: Magazines/Edit/5
        public async Task<IActionResult> Edit(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var magazineModel = await _context.Magazines.FindAsync(id);
            if (magazineModel == null)
            {
                return NotFound();
            }
            return View(magazineModel);
        }

        // POST: Magazines/Edit/5
        // To protect from overposting attacks, enable the specific properties you want to bind to.
        // For more details, see http://go.microsoft.com/fwlink/?LinkId=317598.
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, [Bind("IssueNumber,Id,Title,PublicationYear,IsAvailable")] MagazineModel magazineModel)
        {
            if (id != magazineModel.Id)
            {
                return NotFound();
            }

            if (ModelState.IsValid)
            {
                try
                {
                    _context.Update(magazineModel);
                    await _context.SaveChangesAsync();
                }
                catch (DbUpdateConcurrencyException)
                {
                    if (!MagazineModelExists(magazineModel.Id))
                    {
                        return NotFound();
                    }
                    else
                    {
                        throw;
                    }
                }
                catch (DbUpdateException exception)
                {
                    ModelState.AddModelError(string.Empty,
                        "База відхилила оновлення: " + (exception.InnerException?.Message ?? exception.Message));
                }
                if (ModelState.IsValid)
                {
                    return RedirectToAction(nameof(Index));
                }
            }
            return View(magazineModel);
        }

        // GET: Magazines/Delete/5
        public async Task<IActionResult> Delete(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var magazineModel = await _context.Magazines
                .FirstOrDefaultAsync(m => m.Id == id);
            if (magazineModel == null)
            {
                return NotFound();
            }

            return View(magazineModel);
        }

        // POST: Magazines/Delete/5
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(int id)
        {
            var magazineModel = await _context.Magazines.FindAsync(id);
            if (magazineModel != null)
            {
                _context.Magazines.Remove(magazineModel);
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        private bool MagazineModelExists(int id)
        {
            return _context.Magazines.Any(e => e.Id == id);
        }
    }
}
